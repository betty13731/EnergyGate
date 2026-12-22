<?php

class IndexController extends TNA_Controller_Controller
{
    protected $_model_grp;
    protected $_model_inq;
    protected $_model_dev_grp;
    protected $_model_er;
    protected $_model_en;
    protected $_model_period;
    //public function init()
    //{
        /* Initialize action controller here */
    //}

    public function indexAction()
    {
        $pars = Zend_Registry::get('pars');
        
      	$this->view->headTitle('Потребители');

        $dts = $this->_getParam('dts');
        $page = $this->_getParam('page');
        if (!isset($dts)) {
          $model_inq = $this->_getModelInq();
          $row = $model_inq->getMaxEntrie();
	  //Zend_Debug::dump($row,'rrr');
	  $dts = $row['MAX(inquiry_datetimestamp)'];
        }
        $this->view->dts = $dts;
        $this->view->page = isset($page) ? $page:1;
        $model_grp = $this->_getModelGrp();
        $model_dev_grp = $this->_getModelDevGrp();
        $model_er = $this->_getModelError();
        $model_en = $this->_getModelEnergy();


        $result = $model_grp->fetchEntries($pars);

        $grp = array();
        //$dev = array();
        
	foreach ($result as $entry){
            $id = $entry["group_id"];
            $grp[$id]["group_id"] = $entry["group_id"];
            $dev_to_grp = $model_dev_grp->getDevByGroup($id);
            $dev_count = 0;
            $err_count = 0;
            $ap = 0.0; $an = 0.0; $rp = 0.0; $rn = 0.0;
            foreach ($dev_to_grp as $dev){
                $dev_count++;
		$err_count = $err_count+ $model_er->getErrorByDev($dts,$dev["device_id"]);
                if ( $err_count == 0 ){
                    $ap = $ap+$dev["k"]*$model_en->getEnergyApByDev($dts,$dev["device_id"]);
                    $an = $an+$dev["k"]*$model_en->getEnergyAnByDev($dts,$dev["device_id"]);
                    $rp = $rp+$dev["k"]*$model_en->getEnergyRpByDev($dts,$dev["device_id"]);
                    $rn = $rn+$dev["k"]*$model_en->getEnergyRnByDev($dts,$dev["device_id"]);
                 }

            }
            $grp[$id]["caption"] = $entry["caption"];
            $grp[$id]["dev_count"] = $dev_count;
            $grp[$id]["error"] = $err_count;
            if ( $err_count == 0 ){
                $grp[$id]["ap"] = $ap;
                $grp[$id]["an"] = $an;
                $grp[$id]["rp"] = $rp;
                $grp[$id]["rn"] = $rn;
            } else {
                $grp[$id]["ap"] = "-";
                $grp[$id]["an"] = "-";
                $grp[$id]["rp"] = "-";
                $grp[$id]["rn"] = "-";

              }
        }



	$paginator = Zend_Paginator::factory($grp);
	$paginator->setCurrentPageNumber($this->_getParam('page'));
        $paginator->setItemCountPerPage(20);
        $this->view->paginator = $paginator;

        //$this->view->entries = $model->fetchEntries();
    }

    public function powerAction()
    {
        $this->getHelper('layout')->setLayout('PowerLayout');
        $this->view->headTitle('Профиль мощности');
	$id = (int)$this->_getParam('id');
	$dts = $this->_getParam('dts');
        $page = $this->_getParam('page');
 	if (!isset($dts)) {
          $model_period = $this->_getModelPeriod();
          $row = $model_period->fetchEntries();
	  //Zend_Debug::dump($row,'rrr');
	  $dts = $row[0];
        }
        $this->view->dts = $dts;
        $this->view->page = $page;
        $model_grp = $this->_getModelGrp();
          
        //Zend_Debug::dump($this->view->zones,'rrr');
	      $this->view->id = $id;
        $this->view->caption = 'Профиль мощности для потребителя - '.$model_grp->getGroupNameById($id).' за, <a href="'.$this->view->url(array('controller'=>'period','action'=>'list','rurl'=>'index','id'=>$id), 'default', true).'">'.$this->view->ruMonth(date("m",strtotime($dts)))." ".date("Y",strtotime($dts)).'</a>';
        $result = $model_grp->getPower($dts,$id);
      	$items = array();
        foreach ($result as $row){
          $items[$row["dts"]]["ap"] = (isset($items[$row["dts"]]["ap"]) ? $items[$row["dts"]]["ap"] : 0)+$row['ap'];   
          $items[$row['dts']]['dts'] = date('Y-m-d H:i:s',strtotime($row['dts']));
        }
	$this->view->items = $items;
        //Zend_Debug::dump($items,'fff');
    }
 

    protected function _getModelGrp()
    {
        if (null === $this->_model_grp) {
            require_once APPLICATION_PATH . '/models/Group.php';
            $this->_model_grp = new Model_Group();
        }
        return $this->_model_grp;
    }
    protected function _getModelInq()
    {
        if (null === $this->_model_inq) {
            require_once APPLICATION_PATH . '/models/ListInq.php';
            $this->_model_inq = new Model_ListInq();
        }
        return $this->_model_inq;
    }
    protected function _getModelDevGrp()
    {
        if (null === $this->_model_dev_grp) {
            require_once APPLICATION_PATH . '/models/DevGrp.php';
            $this->_model_dev_grp = new Model_DevGrp();
        }
        return $this->_model_dev_grp;
    }

    protected function _getModelError()
    {
        if (null === $this->_model_er) {
            require_once APPLICATION_PATH . '/models/Error.php';
            $this->_model_er = new Model_Error();
        }
        return $this->_model_er;
    }
    protected function _getModelEnergy()
    {
        if (null === $this->_model_en) {
            require_once APPLICATION_PATH . '/models/Energy.php';
            $this->_model_en = new Model_Energy();
        }
        return $this->_model_en;
    }
    protected function _getModelPeriod()
    {
        if (null === $this->_model_period) {
            require_once APPLICATION_PATH . '/models/Period.php';
            $this->_model_period = new Model_Period();
        }
        return $this->_model_period;
    }


}

