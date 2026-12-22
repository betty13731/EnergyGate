<?php

class DeviceController extends TNA_Controller_Controller
{
    protected $_model_dev;
    protected $_model_inq;
    protected $_model_en;
    protected $_model_er;
    protected $_model_period;
    protected $_model_grp;


    //public function init()
    //{
        /* Initialize action controller here */
    //}

    public function listAction()
    {
	$this->view->headTitle('Приборы');

        $form    = $this->_getDtsForm();

        $dts = $this->_getParam('dts');
        
        if (!isset($dts)) {
          $model_inq = $this->_getModelInq();
          $row = $model_inq->getMaxEntrie();
	  //Zend_Debug::dump($row,'rrr');
	  $dts = $row['MAX(inquiry_datetimestamp)'];
        }
        $this->view->dts = $dts;
        $this->view->page = $this->_getParam('page');
        $model    = $this->_getModelDev();
  
        $dev = array();
        $result = $model->fetchDevices($dts);
	foreach ($result as $entry){
	  // Zend_Debug::dump($entry,'ddd');
           $id = $entry["device_id"];
           $dev[$id]["device_id"] = $entry["device_id"];
           $dev[$id]["caption"] = $entry["caption"];
           $dev[$id]["addr"] = $entry["addr"];
           $dev[$id]["com_port"] = $entry["com_port"];
           $dev[$id]["speed"] = $entry["speed"];
           $dev[$id]["parity"] = $entry["parity"];
           $dev[$id]["password"] = $entry["password"];
           $dev[$id]["ktu"] = $entry["ktu"];
           $dev[$id]["kti"] = $entry["kti"];
           $dev[$id]["klf"] = $entry["klf"];
           $dev[$id]["cnst"] = $entry["cnst"];
           $dev[$id]["error"] = $entry["error"];
           $dev[$id]["ap"] = $entry["ap"];
           $dev[$id]["an"] = $entry["an"];
           $dev[$id]["rp"] = $entry["rp"];
           $dev[$id]["rn"] = $entry["rn"];        
           $dev[$id]["sum_ap"] = $entry["sum_ap"];   
           $dev[$id]["dts"] = $entry["dts"];           
        }
        
        //Zend_Debug::dump($dev,'ddd'); 
	$paginator = Zend_Paginator::factory($dev);
	$paginator->setCurrentPageNumber($this->_getParam('page'));
        $paginator->setItemCountPerPage(20);
        $this->view->paginator = $paginator;

        //$this->view->entries = $model->fetchEntries();
        $this->view->form = $form;
    }

    public function listbygroupAction()
    {
	$this->view->headTitle('Приборы по потребителю');

        //$form    = $this->_getDtsForm();

        $dts = $this->_getParam('dts');
        $grp = $this->_getParam('id');
        if (!isset($dts)) {
          $model_inq = $this->_getModelInq();
          $row = $model_inq->getMaxEntrie();
	  //Zend_Debug::dump($row,'rrr');
	  $dts = $row['MAX(inquiry_datetimestamp)'];
        }
        $this->view->dts = $dts;

        $model_en = $this->_getModelEnergy();
        $model_grp = $this->_getModelGrp();

        $this->view->group = $model_grp->getGroupNameById($grp);

        $model    = $this->_getModelDev();
        $model_er = $this->_getModelError();

        $dev = array();
        $result = $model->fetchDevEntriesByGroup($dts,$grp);
	foreach ($result as $entry){
	   //Zend_Debug::dump($entry,'ddd');
           $id = $entry["device_id"];
           $dev[$id]["device_id"] = $id;
           $dev[$id]["caption"] = $entry["caption"];
           $dev[$id]["addr"] = $entry["addr"];
           $dev[$id]["com_port"] = $entry["com_port"];
           $dev[$id]["speed"] = $entry["speed"];
           $dev[$id]["parity"] = $entry["parity"];
           $dev[$id]["password"] = $entry["password"];
           $dev[$id]["ktu"] = $entry["ktu"];
           $dev[$id]["kti"] = $entry["kti"];
           $dev[$id]["k"] = $entry["k"];
           $dev[$id]["klf"] = $entry["klf"];
           $dev[$id]["cnst"] = $entry["cnst"];
           $dev[$id]["error"] = $model_er->getErrorByDev($dts,$id);
           $dev[$id]["ap"] = $model_en->getEnergyApByDev($dts,$id);
           $dev[$id]["an"] = $model_en->getEnergyAnByDev($dts,$id);
           $dev[$id]["rp"] = $model_en->getEnergyRpByDev($dts,$id);
           $dev[$id]["rn"] = $model_en->getEnergyRnByDev($dts,$id);
         
        }
        //Zend_Debug::dump($dev,'ddd'); 
	$paginator = Zend_Paginator::factory($dev);
	$paginator->setCurrentPageNumber($this->_getParam('page'));
        $paginator->setItemCountPerPage(20);
        $this->view->paginator = $paginator;

        //$this->view->entries = $model->fetchEntries();
        $this->view->form = $form;
    }


    public function powerAction()
    {
        $this->getHelper('layout')->setLayout('PowerLayout');
        $this->view->headTitle('Профиль мощности');
	      $id = (int)$this->_getParam('id');
	      $dts = $this->_getParam('dts');
        $page = $this->_getParam('page');
   // необходимый параметр     
        $elv = $this->_getParam('elv');
        if (!isset($elv)) {
            $elv = 'ap';
        }
 	      if (!isset($dts)) {
          $model_period = $this->_getModelPeriod();
          $row = $model_period->fetchEntries();
	  //Zend_Debug::dump($row,'rrr');
	        $dts = $row[0];
        }
        $this->view->dts = $dts;
        $this->view->page = $page;
        $this->view->elv = $elv;
        $model = $this->_getModelDev();
        //Zend_Debug::dump($this->view->zones,'rrr');
	$this->view->id = $id;
        $this->view->caption = 'Значения '.$this->view->nameElv($elv).' для прибора - '.$model->getDevNameById($id).' за, <a href="'.$this->view->url(array('controller'=>'period','action'=>'list','rurl'=>'device','id'=>$id,'elv'=>$elv), 'default', true).'">'.$this->view->ruMonth(date("m",strtotime($dts)))." ".date("Y",strtotime($dts)).'</a>';
        $result = $model->getPower($dts,$id,$elv);
	$items = array();
        foreach ($result as $row){
          $items[$row['dts']][$elv]= $items[$row['dts']][$elv] + $row[$elv];   
          $items[$row['dts']]['dts'] = date('Y-m-d H:i:s',strtotime($row['dts']));
        }
	$this->view->items = $items;
        //Zend_Debug::dump($items,'fff');

    }
    
   public function editAction()
    {  
      $this->_helper->layout->disableLayout();
      $this->_helper->viewRenderer->setNoRender(true);
         
      if ($this->getRequest()->isXmlHttpRequest()) {
            $klf = $this->_getParam('klf');
            $dev_id = (int)$this->_getParam('dev_id');
            $model    = $this->_getModelDev();
            $dev = $model->getDevEntriesById($dev_id);
              
            if ($dev_id !== false) {
                if (is_numeric($klf) and $klf >= 1 and $klf <= 2) {
                    $dev->klf = $klf;
                    $dev->save();
                }
                $dev = $model->getDevEntriesById($dev_id);
                echo "{klf: '".$dev['klf']."'}";              
            }
      }
      else {
            $this->getResponse()-> setHttpResponseCode(404)
                                -> sendHeaders();          
            return false;
      }
    } 
    protected function _getModelDev()
    {
        if (null === $this->_model_dev) {
            require_once APPLICATION_PATH . '/models/Device.php';
            $this->_model_dev = new Model_Device();
        }
        return $this->_model_dev;
    }

    protected function _getModelInq()
    {
        if (null === $this->_model_inq) {
            require_once APPLICATION_PATH . '/models/ListInq.php';
            $this->_model_inq = new Model_ListInq();
        }
        return $this->_model_inq;
    }

    protected function _getModelEnergy()
    {
        if (null === $this->_model_en) {
            require_once APPLICATION_PATH . '/models/Energy.php';
            $this->_model_en = new Model_Energy();
        }
        return $this->_model_en;
    }

    protected function _getModelError()
    {
        if (null === $this->_model_er) {
            require_once APPLICATION_PATH . '/models/Error.php';
            $this->_model_er = new Model_Error();
        }
        return $this->_model_er;
    }

    protected function _getModelPeriod()
    {
        if (null === $this->_model_period) {
            require_once APPLICATION_PATH . '/models/Period.php';
            $this->_model_period = new Model_Period();
        }
        return $this->_model_period;
    }
    protected function _getModelGrp()
    {
        if (null === $this->_model_grp) {
            require_once APPLICATION_PATH . '/models/Group.php';
            $this->_model_grp = new Model_Group();
        }
        return $this->_model_grp;
    }

    protected function _getDtsForm()
    {
        require_once APPLICATION_PATH . '/forms/DtsPicker.php';
        $form = new Form_DtsPicker();
        $form->setAction($this->_helper->url('sign'));
        return $form;
    }


}
