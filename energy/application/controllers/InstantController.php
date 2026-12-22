<?php

class InstantController extends TNA_Controller_Controller
{
    protected $_model_instant;
 
    public function listAction()
    { 
       $page = $this->_getParam('page');
    
        $this->view->page = isset($page) ? $page:1;
        $model_instant = $this->_getModelInstant();
        $dev = array();
        $result = $model_instant->fetchLastInstant();
        $sum =0;
        $sum1 =0;
        foreach ($result as $entry){
	  // Zend_Debug::dump($entry,'ddd');
           
             if ($entry["tag_id"] == 10){
               $id = $entry["device_id"];
               $dev[$id]["device_id"] = $entry["device_id"];
               $dev[$id]["caption"] = $entry["caption"];
               $dev[$id]["dts"] = $entry["datetimestamp"];
               $dev[$id]["color"] = $entry["color"];
               $dev[$id]["ap"] = $entry["ap"];   
               $dev[$id]["u1"] = 0;            
               if ($entry["device_id"] ==270) $sum = $sum +  $entry["ap"];  
  		if ($entry["device_id"] ==271) $sum = $sum +  $entry["ap"];  
		if ($entry["device_id"] ==272) $sum = $sum +  $entry["ap"];
		if ($entry["device_id"] ==383) $sum = $sum +  $entry["ap"];
		if ($entry["device_id"] ==416) $sum = $sum +  $entry["ap"];
		if ($entry["device_id"] ==417) $sum = $sum +  $entry["ap"];          
              
		if ($entry["device_id"] >=177 and $entry["device_id"] <=181) $sum1 = $sum1 +  $entry["ap"]; 
		if ($entry["device_id"] ==412) $sum1 = $sum1 +  $entry["ap"];
            }               
        }
        foreach ($result as $entry){
           if ($entry["tag_id"] == 11){
               $id = $entry["device_id"];             
               $dev[$id]["u1"] = $entry["ap"]*1000;           
           }               
        }
        $id =998;
        $dev[$id]["device_id"] = $id;
        $dev[$id]["caption"] = "—уммарна€ мощность,к¬т";
        $dev[$id]["dts"] = "";
        $dev[$id]["ap"] = $sum ;  
        $id =999;
        $dev[$id]["device_id"] = $id;
        $dev[$id]["caption"] = "—умма";
        $dev[$id]["dts"] = "";
        $dev[$id]["ap"] = $sum1 ;  
    
       // Zend_Debug::dump($dev,'ddd'); 
	      $paginator = Zend_Paginator::factory($dev);
	      $paginator->setCurrentPageNumber($this->_getParam('page'));
        $paginator->setItemCountPerPage(500);
        $this->view->paginator = $paginator;  
        $this->view->dev = $dev;
    }
  
    protected function _getModelInstant()
    {
        if (null === $this->_model_instant) {
            require_once APPLICATION_PATH . '/models/Instant.php';
            $this->_model_instant = new Model_Instant();
        }
        return $this->_model_instant;
    }
    
}
