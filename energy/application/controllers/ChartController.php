<?php

class ChartController extends TNA_Controller_Controller
{
    protected $_model_grp;
    protected $_model_inq;
    protected $_model_dev_grp;
    protected $_model_er;
    protected $_model_en;

    //public function init()
    //{
        /* Initialize action controller here */
    //}

    public function barAction()
    {
        $this->getHelper('layout')->setLayout('PowerLayout');
        $this->view->headTitle('средне часовое потребление');

	      $id = (int)$this->_getParam('d');
	//echo "uuID".$id."fff";
	      $dts = $this->_getParam('dts');
        $page = $this->_getParam('page');
        $elv = $this->_getParam('elv');
        if (!isset($elv)){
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

        //прибор
        if ($this->_hasParam('d'))  { 

        $model = $this->_getModelDev();
        //Zend_Debug::dump($this->view->zones,'rrr');
	$this->view->id = $id;
        $this->view->con = 'device';
        $this->view->caption = 'График средне-часовых значений '.$this->view->nameElv($elv).(($elv!='cosf') ? ' [МВт] ' : '').' для прибора - '.$model->getDevNameById($id).' за, '.$this->view->ruMonth(date("m",strtotime($dts)))." ".date("Y",strtotime($dts));
        $result = $model->getPower($dts,$id,$elv);
	$items = array();
        foreach ($result as $row){
          $items[$row['dts']][$elv]= $items[$row['dts']][$elv] + $row[$elv];   
          $items[$row['dts']]['dts'] = date('Y-m-d H:i:s',strtotime($row['dts']));
        }
	//$this->view->items = $items;
	foreach ($items as $item) {
            $avgHour[(int)date('H',strtotime($item['dts']))]["sum"] = $avgHour[(int)date('H',strtotime($item['dts']))]["sum"] + $item[$elv]; 
            $avgHour[(int)date('H',strtotime($item['dts']))]["count"] = $avgHour[(int)date('H',strtotime($item['dts']))]["count"] + 1;
            }
        $this->view->avgHours = $avgHour;
        //Zend_Debug::dump($items,'dddd');
        } //прибор

        else {
        $id = (int)$this->_getParam('g');
        $model_grp = $this->_getModelGrp();
         //Zend_Debug::dump($this->view->zones,'rrr');
	$this->view->id = $id;
        $this->view->con = 'index';
        $this->view->caption = 'График средне-часовых значений профиля мощности [МВт] для потребителя - '.$model_grp->getGroupNameById($id).' за, '.$this->view->ruMonth(date("m",strtotime($dts)))." ".date("Y",strtotime($dts));
        $result = $model_grp->getPower($dts,$id);
	$items = array();
        foreach ($result as $row){
          $items[$row['dts']]['ap']= $items[$row['dts']][$elv] + $row[$elv];   
          $items[$row['dts']]['dts'] = date('Y-m-d H:i:s',strtotime($row['dts']));
        }
	//$this->view->items = $items;
	foreach ($items as $item) {
            $avgHour[(int)date('H',strtotime($item['dts']))]["sum"] = $avgHour[(int)date('H',strtotime($item['dts']))]["sum"] + $item[$elv]; 
            $avgHour[(int)date('H',strtotime($item['dts']))]["count"] = $avgHour[(int)date('H',strtotime($item['dts']))]["count"] + 1;
            }
        $this->view->avgHours = $avgHour;

        //Zend_Debug::dump($this->view->avgHours,'ggggg');
	}

 //Zend_Debug::dump($this->view->avgHours,'ggggg');
    } 
public function bardayAction()
    {
        $this->getHelper('layout')->setLayout('PowerLayout');
        $this->view->headTitle('почасовое потребление');

	      $id = (int)$this->_getParam('d');
	//echo "uuID".$id."fff";
	      $dts = $this->_getParam('dts');
        $page = $this->_getParam('page');
        $elv = $this->_getParam('elv');
        if (!isset($elv)){
           $elv = 'ap';
        }
 	if (!isset($dts)) {
          $model_period = $this->_getModelPeriod();
          $row = $model_period->fetchEntries();
	//  Zend_Debug::dump($row,'rrr');
	         $dts = $row[0];
        }
        $this->view->dts = $dts;
        $this->view->page = $page;
        $this->view->elv = $elv;
        //прибор
        if ($this->_hasParam('d'))  { 

        $model = $this->_getModelDev();
       // $model_zone= $this->_getModelZone();
        //$this->view->zones = $model_zone->fetchEntries($dts);
        //Zend_Debug::dump($this->view->zones,'rrr');
	      $this->view->id = $id;
        $this->view->con = 'device';
        $this->view->caption = 'График почасовых значений '.$this->view->nameElv($elv).(($elv!='cosf') ? ' [МВт] ' : '').' для прибора - '.$model->getDevNameById($id).' за '.date("d-m-Y",strtotime($dts)).'г.';
        $result = $model->getPowerDay($dts,$id,$elv);
	      $avgHour = array();
        foreach ($result as $row){
          $avgHour[(int)date('H',strtotime($row['dts']))]["sum"]= $row[$elv];   
          $avgHour[(int)date('H',strtotime($row['dts']))]["count"] = 1;
        }
    
        $this->view->avgHours = $avgHour;
        //Zend_Debug::dump($this->view->avgHours,'ggg');
        $this->render('bar');
        } //прибор
        
        else {
        $id = (int)$this->_getParam('g');
        $model_grp = $this->_getModelGrp();
       // $model_zone= $this->_getModelZone();
        //$this->view->zones = $model_zone->fetchEntries($dts);
        //Zend_Debug::dump($this->view->zones,'rrr');
	      $this->view->id = $id;
        $this->view->con = 'index';
        $this->view->caption = 'График почасовых значений профиля мощности [МВт] для потребителя - '.$model_grp->getGroupNameById($id).' за '.date("d-m-Y",strtotime($dts)).' г.';
        $result = $model_grp->getPowerDay($dts,$id,$elv);
        $avgHour = array();
        foreach ($result as $row){
          $avgHour[(int)date('H',strtotime($row['dts']))]["sum"]= $avgHour[(int)date('H',strtotime($row['dts']))]["sum"]+$row[$elv];   
          $avgHour[(int)date('H',strtotime($row['dts']))]["count"] = 1;
        }
         $this->view->avgHours = $avgHour;
         $this->render('bar');
        //Zend_Debug::dump($this->view->avgHours,'ggggg');
	}
    } 
public function barsumAction()
    {
        $this->getHelper('layout')->setLayout('PowerLayout');
        $this->view->headTitle('месячное потребление');

	      $id = (int)$this->_getParam('d');
	//echo "uuID".$id."fff";
	      $dts = $this->_getParam('dts');
        $page = $this->_getParam('page');
        $elv = $this->_getParam('elv');
        if (!isset($elv)){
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
        
        //прибор
        if ($this->_hasParam('d'))  { 

        $model = $this->_getModelDev();
       // $model_zone= $this->_getModelZone();
        //$this->view->zones = $model_zone->fetchEntries($dts);
        //Zend_Debug::dump($this->view->zones,'rrr');
	      $this->view->id = $id;
        $this->view->con = 'device';
        $this->view->caption = 'График суточных значений '.$this->view->nameElv($elv).(($elv!='cosf') ? ' [МВт] ' : '').' для прибора - '.$model->getDevNameById($id).' за '.$this->view->ruMonth(date("m",strtotime($dts)))." ".date("Y",strtotime($dts));
        $result = $model->getPower($dts,$id,$elv);
	      $avgHour = array();
         foreach ($result as $row){
          $items[(int)date('d',strtotime($row['dts']))]['sum']= (isset($items[(int)date('d',strtotime($row['dts']))]['sum'])? $items[(int)date('d',strtotime($row['dts']))]['sum'] : 0);
          $items[(int)date('d',strtotime($row['dts']))]['sum']= $items[(int)date('d',strtotime($row['dts']))]['sum']+$row[$elv];   
          $items[(int)date('d',strtotime($row['dts']))]["dts"] = $row['dts'];
        }
         $this->view->items = $items;
        //Zend_Debug::dump($this->view->avgHours,'ggg');
        } //прибор
        
        else {
        $id = (int)$this->_getParam('g');
        $model_grp = $this->_getModelGrp();
       // $model_zone= $this->_getModelZone();
        //$this->view->zones = $model_zone->fetchEntries($dts);
        //Zend_Debug::dump($this->view->zones,'rrr');
	      $this->view->id = $id;
        $this->view->con = 'index';
        $this->view->caption = 'График суточных значений профиля мощности [МВт] для потребителя - '.$model_grp->getGroupNameById($id).' за '.$this->view->ruMonth(date("m",strtotime($dts)))." ".date("Y",strtotime($dts));
        $result = $model_grp->getPower($dts,$id,$elv);
        $items = array();
        foreach ($result as $row){
          $items[(int)date('d',strtotime($row['dts']))]['sum']= (isset($items[(int)date('d',strtotime($row['dts']))]['sum'])? $items[(int)date('d',strtotime($row['dts']))]['sum'] : 0);
          $items[(int)date('d',strtotime($row['dts']))]['sum']= $items[(int)date('d',strtotime($row['dts']))]['sum']+$row[$elv];   
          $items[(int)date('d',strtotime($row['dts']))]["dts"] = $row['dts'];
        }
         $this->view->items = $items;
        //Zend_Debug::dump($this->view->items,'ggggg');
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


}